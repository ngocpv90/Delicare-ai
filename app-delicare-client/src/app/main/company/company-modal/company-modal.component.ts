import { Component, Input, OnInit } from '@angular/core';
import {
  UntypedFormBuilder,
  UntypedFormGroup,
  Validators,
} from '@angular/forms';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { toFormData } from 'src/app/helpers/common-helper';
import { STRING_EMPTY } from 'src/app/helpers/constant-helper';
import { CompanyService } from 'src/app/services/company.service';
import { NotifyService } from 'src/app/shared/notify.service';
import { RECORD_STATUSES } from '../../organization-unit/org-options';

// adm-company create / edit. Sends every CompanyRequest field (Update overwrites):
// Id, Code, Name, TaxCode, Address, Phone, Email, Status, Note.
@Component({
  selector: 'app-company-modal',
  templateUrl: './company-modal.component.html',
})
export class CompanyModalComponent implements OnInit {
  @Input() public title = STRING_EMPTY;
  @Input() public data: any;
  public formGroup!: UntypedFormGroup;
  public isLoading = false;
  public submitted = false;
  public readonly statuses = RECORD_STATUSES;

  constructor(
    private formBuilder: UntypedFormBuilder,
    private companyService: CompanyService,
    private notify: NotifyService,
    private activeModal: NgbActiveModal
  ) {}

  public ngOnInit(): void {
    this.formGroup = this.formBuilder.group({
      id: [STRING_EMPTY],
      code: [STRING_EMPTY, [Validators.required]],
      name: [STRING_EMPTY, [Validators.required]],
      taxCode: [STRING_EMPTY],
      phone: [STRING_EMPTY],
      email: [STRING_EMPTY, [Validators.email]],
      status: ['Active', [Validators.required]],
      address: [STRING_EMPTY],
      note: [STRING_EMPTY],
    });
    if (this.data) {
      this.isLoading = true;
      this.companyService.getById(this.data.id).subscribe(
        (data) => {
          if (data.responseCode === 200) {
            this.formGroup.patchValue(data.data);
          } else {
            this.notify.error(data.responseMessage);
          }
        },
        () => {
          this.isLoading = false;
          this.notify.error();
        },
        () => {
          this.isLoading = false;
        }
      );
    }
  }

  public isInvalid(name: string): boolean {
    const control = this.formGroup.controls[name];
    return control.invalid && (this.submitted || control.dirty || control.touched);
  }

  public destroyModal(reLoad: boolean): void {
    this.activeModal.close({ reLoad });
  }

  public submitForm(): void {
    this.submitted = true;
    if (!this.formGroup.valid) {
      return;
    }
    const v = this.formGroup.value;
    const params = {
      id: v.id || STRING_EMPTY,
      code: (v.code ?? STRING_EMPTY).trim(),
      name: (v.name ?? STRING_EMPTY).trim(),
      taxCode: (v.taxCode ?? STRING_EMPTY).trim(),
      phone: (v.phone ?? STRING_EMPTY).trim(),
      email: (v.email ?? STRING_EMPTY).trim(),
      status: v.status ?? STRING_EMPTY,
      address: v.address ?? STRING_EMPTY,
      note: v.note ?? STRING_EMPTY,
    };
    this.isLoading = true;
    const formData = toFormData(params);
    const request = params.id ? this.companyService.update(formData) : this.companyService.insert(formData);
    request.subscribe(
      (data) => {
        if (data.responseCode === 200) {
          this.notify.success(data.responseMessage);
          this.destroyModal(true);
        } else {
          this.notify.error(data.responseMessage);
        }
      },
      () => {
        this.isLoading = false;
        this.notify.error();
      },
      () => {
        this.isLoading = false;
      }
    );
  }
}
